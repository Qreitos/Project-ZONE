package io.github.qreitos.projectzone.backend;

import io.github.qreitos.projectzone.backend.support.PostgreSqlTestResource;
import io.quarkus.test.common.QuarkusTestResource;
import io.quarkus.test.junit.QuarkusTest;
import org.junit.jupiter.api.Test;

import static io.restassured.RestAssured.get;
import static org.hamcrest.Matchers.equalTo;

@QuarkusTest
@QuarkusTestResource(PostgreSqlTestResource.class)
public class HealthEndpointTest {
    @Test
    public void healthEndpointsAreUp() {
        for (String suffix : new String[]{"", "/live", "/ready", "/started"}) {
            get("/q/health" + suffix).then().statusCode(200).body("status", equalTo("UP"));
        }
    }
}
